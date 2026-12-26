import { Form } from 'antd'
import { useTranslation } from 'react-i18next'
import { textColumn } from '../../components/columns'
import { Field, SwitchField, TextField } from '../../components/fields'
import { PickList } from '../../components/PickList'
import { ResourcePage } from '../../components/ResourcePage'
import { StatusTag } from '../../components/StatusTag'
import { toReference } from '../../services/pickLists'
import { categories, type Category, type CategoryInput } from '../../services/settings'

export function CategoriesPage() {
  const { t, i18n } = useTranslation()
  const yesNo = (yes: boolean) => t(yes ? 'assignmentTypes.yes' : 'assignmentTypes.no')

  return (
    <ResourcePage<Category, CategoryInput>
      resource={categories}
      title={t('categories.title')}
      addLabel={t('categories.add')}
      searchHint={t('roles.search')}
      canEdit
      columns={[
        {
          key: 'name',
          title: t('field.name'),
          render: (_, category) => (
            <>
              <strong>{toReference(category, i18n.language).name}</strong>
              <div className="secondary">
                {category.parent ? toReference(category.parent, i18n.language).name : t('categories.mainGroup')}
              </div>
            </>
          ),
        },
        textColumn('vat', t('categories.vat'), (category) => yesNo(category.vatApplicableByDefault)),
        textColumn('supplier', t('categories.supplier'), (category) => yesNo(category.requiresSupplier)),
        textColumn('policyVersion', t('categories.policyVersion'), (category) => String(category.policyVersion)),
        {
          key: 'isActive',
          title: t('field.status'),
          render: (_, { isActive, isGroupActive }) => (
            <StatusTag
              look={isActive && isGroupActive ? 'good' : 'off'}
              label={t(!isActive ? 'status.inactive' : isGroupActive ? 'status.active' : 'categories.groupOff')}
            />
          ),
        },
      ]}
      newInput={{ isActive: true, vatApplicableByDefault: true, requiresSupplier: false, advanceNeedsQuotation: false, isFine: false }}
      toInput={(category) => ({ ...category, parentId: category.parent?.id ?? null })}
      fields={(category) => <CategoryFields category={category} />}
    />
  )
}

function CategoryFields({ category }: { category: Category | undefined }) {
  const { t, i18n } = useTranslation()
  const parentId = Form.useWatch<number | null | undefined>('parentId')
  return (
    <>
      <TextField name="nameEn" label={t('field.nameEn')} required ltr maxLength={100} />
      <TextField name="nameAr" label={t('field.nameAr')} required maxLength={100} />
      <Field name="parentId" label={t('categories.group')} help={t('categories.groupHelp')}>
        <PickList
          kind="expense-category-groups"
          current={category?.parent && toReference(category.parent, i18n.language)}
        />
      </Field>
      <TextField name="description" label={t('field.description')} maxLength={300} />
      <SwitchField name="vatApplicableByDefault" label={t('categories.vat')} help={t('categories.vatHelp')} />
      <SwitchField name="requiresSupplier" label={t('categories.supplier')} help={t('categories.supplierHelp')} />
      <SwitchField name="advanceNeedsQuotation" label={t('categories.quotation')} help={t('categories.quotationHelp')} />
      {/* An item follows its group. */}
      {!parentId && <SwitchField name="isFine" label={t('categories.fine')} help={t('categories.fineHelp')} />}
      <SwitchField name="isActive" label={t('status.active')} />
    </>
  )
}
